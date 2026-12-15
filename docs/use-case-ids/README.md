# Use case ids: old and new numbers (14/12/2026)

The use cases of SAWP are numbered **UC-01 to UC-59 without gaps**, in the order of the SRS (Report 3, sections 2.1 to 2.10). Before, the
numbers ran to UC-69 with gaps (retired use cases) and out of order. Only the ids changed: the use cases, their text, the business rules
(BR) and the messages (MSG) keep their names and numbers. Reports 2, 3, 4 and 7 as submitted use the new ids.

**Warning: most numbers now mean another use case.** UC-07 was "Create Student Record" and is now "View Student Profile". Only UC-01 to
UC-05 and UC-20 kept their number. Before you write or read an id, check it against its name.

## Files

| File | Use |
| --- | --- |
| `uc_id_map.tsv` | The full map: old id, new id (`-` = retired), name, description, actors, feature, SRS section, why it was retired, what the old number means now and what the new number meant before |
| `convert_uc_ids.py` | Changes the ids of text files (code, Markdown, TSV) in one pass |
| `lines_to_update.tsv` | Every line of this repository with an old id (`main`, 14/12/2026): file, line, the use cases it names (old → new) and its text |
| `converted_files.tsv` | Written by the script: the files already converted |

## How to change a file

1. **Find out which numbering it has.** Look at an id with its name: "UC-53 Manage User Accounts" is old, "UC-54 Manage User Accounts" is new.
2. **Change all ids of a file in one pass**, never one id after the other: UC-06 → UC-07 and then UC-07 → UC-08 ends wrong.
3. **Never run it twice on the same file.** The script remembers the files it changed; commit `converted_files.tsv` with them.
4. **Retired ids need a person.** The script leaves them and lists them: remove the id or write the sentence again.
5. **Ranges** stay ranges: "UC-37 to UC-42" is "UC-38 to UC-43". Check a range that had a retired id inside or at its end.
6. **Test names** (`GAP_05_UC54_57_…`): rename the test, then the evidence of Report 5.1 that names it.
7. **Leave records alone:** old commit messages, Jira history, migrations and submitted documents stay as they are.

```bash
python3 docs/use-case-ids/convert_uc_ids.py --check path/to/file.cs     # shows the changes
python3 docs/use-case-ids/convert_uc_ids.py --write path/to/file.cs     # writes them
```

## Every use case: old id, new id, description

In the order of the old ids. The last column is the trap: what a reader finds today under the old number.

| Old id and name | New id and name | Description | The old number now means |
| --- | --- | --- | --- |
| UC-01 Login | **UC-01** Login | Authenticates an active user account and directs the signed-in user to the workspace permitted by their assigned role. | the same use case |
| UC-02 View Profile | **UC-02** View Profile | Displays the signed-in user profile, role badge, account status, and linked guardian or staff profile details relevant to the user role. | the same use case |
| UC-03 Update Profile | **UC-03** Update Profile | Allows an authenticated user to update permitted personal profile fields and contact information. | the same use case |
| UC-04 Change Password | **UC-04** Change Password | Allows an authenticated user to change their own account password, including the replacement of the temporary password that the deployment operator sets for a System Administrator account (BR-80). | the same use case |
| UC-05 Logout | **UC-05** Logout | Ends the current authenticated session and clears client authentication state. | the same use case |
| UC-06 View Student Profile | **UC-07** View Student Profile | Displays student profile details, class placement, homeroom teacher, and linked guardian information within the viewer's authorized data scope. | UC-06 Forgot and Reset Password |
| UC-07 Create Student Record | **UC-08** Create Student Record | Creates a SAWP record for a student who is already enrolled in the school and activates the record when ready. | UC-07 View Student Profile |
| UC-08 Update Student Record | **UC-09** Update Student Record | Updates permitted administrative information for an existing student record while preserving operational history. | UC-08 Create Student Record |
| UC-09 Import Student Records | **UC-10** Import Student Records | Imports new students with their primary guardian, and updates existing students and their primary guardian, from school-provided Excel (.xlsx) templates, each in its own dialog, without creating login accounts. | UC-09 Update Student Record |
| UC-10 Link or Unlink Guardian to Student | **UC-11** Link or Unlink Guardian to Student | Maintains the relationship between a student record and one or more Parent profiles, including primary contact designation. | UC-10 Import Student Records |
| UC-11 Update Contact Information | **UC-12** Update Contact Information | Updates guardian contact details (phone number, address, relationship, and school-managed email updates) used for home-school communication. | UC-11 Link or Unlink Guardian to Student |
| UC-12 View Student Administrative History | **UC-13** View Student Administrative History | Shows the administrative history of a student in one tab of the student detail: class assignments, attendance counts, recent requests and lunch registrations, and for school staff the changes made to the student record. | UC-12 Update Contact Information |
| UC-13 Manage School Years | **UC-15** Manage School Years | Creates, activates, updates, and archives school-year records. A new school year starts in Draft state; its classes and class assignments are set up, normally by import (UC-21 Import Class Assignments), reviewed class by class (UC-16 Manage Classes), and the year is then activated (BR-72). | UC-13 View Student Administrative History |
| UC-14 Manage Classes | **UC-16** Manage Classes | Creates and maintains classes for a school year, and marks each class of a Draft school year as reviewed before the year is activated (UC-15 Manage School Years, BR-72). Classes are created by import (UC-21 Import Class Assignments) or manually. | UC-14 Create Parent Accounts |
| UC-15 Assign Teacher | **UC-17** Assign Teacher | Assigns the homeroom Teacher of a class, replaces or removes them; a change takes effect at once. | UC-15 Manage School Years |
| UC-16 Assign Students to Class | **UC-18** Assign Students to Class | Assigns one or more active students to a class in the selected school year. | UC-16 Manage Classes |
| UC-17 View Class Roster | **UC-19** View Class Roster | Displays the current student roster, gender/boarding summary, and primary guardian contact details for an authorized class or homeroom class. | UC-17 Assign Teacher |
| UC-18 Manage Class Schedule | **retired**, no new id | Creates and updates the weekly schedule for a class. | UC-18 Assign Students to Class |
| UC-19 View Child or Class Schedule | **retired**, no new id | Displays the current class schedule to Parent and school staff. | UC-19 View Class Roster |
| UC-20 Manage School Calendar | **UC-20** Manage School Calendar | Maintains official school days, holidays, and makeup school days across single dates or date ranges for attendance and lunch validation. | the same use case |
| UC-21 Record Daily Attendance | **UC-22** Record Daily Attendance | Records the morning or afternoon attendance of the students in the Teacher’s assigned class. A Morning excused absence recorded before the kitchen cutoff cancels the student’s lunch meal of the day. | UC-21 Import Class Assignments |
| UC-22 Edit Attendance Record | **UC-23** Edit Attendance Record | Office Staff correct a locked attendance record, or fill in the attendance of a past school day that has no submitted sheet, always with a reason. They can also unlock the sheet of a past school day so that the homeroom Teacher saves it again. | UC-22 Record Daily Attendance |
| UC-23 View Class Attendance | **UC-24** View Class Attendance | Displays the attendance sheet and counts of an authorized class. The Teacher records contact notes for unexcused absences and asks Office Staff to unlock a locked sheet; Office Staff can view the list of unexcused absences that have no contact note yet. | UC-23 Edit Attendance Record |
| UC-24 View Child Attendance | **UC-25** View Child Attendance | Allows a Parent to review monthly and daily attendance status, session details, and summary counts for a linked child. | UC-24 View Class Attendance |
| UC-25 Submit Leave or Absence Request | **UC-26** Submit Leave or Absence Request | Allows a Parent to submit, edit/resubmit, cancel, or withdraw a leave request with session selection, meal-retention option, and supporting attachments for a linked child. | UC-25 View Child Attendance |
| UC-26 Review Routine Leave Request | **UC-27** Review Routine Leave Request | Allows the Teacher to review routine absence requests for their class. | UC-26 Submit Leave or Absence Request |
| UC-27 Approve or Reject Escalated Leave Request | **UC-28** Approve or Reject Escalated Leave Request | Handles leave requests requiring higher-level authorization. | UC-27 Review Routine Leave Request |
| UC-28 Generate Attendance Summary | **UC-29** Generate Attendance Summary | Produces operational attendance summaries and daily attendance matrices by class and date range. | UC-28 Approve or Reject Escalated Leave Request |
| UC-29 Register Child for Lunch | **UC-30** Register Child for Lunch | Registers a linked child for school lunch on one or more open service dates before the daily cutoff. Every registered student receives the menu served that day (BR-75). | UC-29 Generate Attendance Summary |
| UC-30 Cancel Lunch Registration | **UC-31** Cancel Lunch Registration | Cancels a linked child's active daily lunch registration before the configured cutoff time. | UC-30 Register Child for Lunch |
| UC-31 View Child Lunch Calendar | **UC-32** View Child Lunch Calendar | Displays a linked child's monthly lunch-service calendar, daily menu, cutoff times, and registration/cancellation statuses. | UC-31 Cancel Lunch Registration |
| UC-32 Manage Lunch Service Days | **UC-33** Manage Lunch Service Days | Configures lunch service availability, cutoff times, and daily menus, and locks or unlocks daily meal counts for kitchen operations. | UC-32 View Child Lunch Calendar |
| UC-33 View Daily Meal List and Count | **UC-34** View Daily Meal List and Count | Provides Service Staff and authorized staff with the live daily meal headcount board, class breakdown, and student-level meal list needed for kitchen operations. | UC-33 Manage Lunch Service Days |
| UC-34 Adjust Lunch Registration | **UC-35** Adjust Lunch Registration | Allows Service Staff to inspect meal-change logs and restore a cancelled meal registration (including exceptional post-cutoff restoration with mandatory reason). | UC-34 View Daily Meal List and Count |
| UC-35 Generate Lunch Service Summary | **UC-36** Generate Lunch Service Summary | Produces daily class-by-class and period-based lunch-registration and meal-count summaries for kitchen operations and school oversight. | UC-35 Adjust Lunch Registration |
| UC-36 Submit Class Transfer Request | **UC-37** Submit Class Transfer Request | Allows a Parent to request that a linked child be moved to another class within the same grade. | UC-36 Generate Lunch Service Summary |
| UC-37 Review Class Transfer Request | **UC-38** Review Class Transfer Request | Allows Office Staff to verify, request amendment, endorse to the School Board, or reject a submitted class-transfer request. | UC-37 Submit Class Transfer Request |
| UC-38 Approve or Reject Class Transfer Request | **UC-39** Approve or Reject Class Transfer Request | Allows the School Board to approve or reject an endorsed class-transfer request (and other Board-level administrative requests). | UC-38 Review Class Transfer Request |
| UC-39 Apply Approved Class Transfer | **UC-40** Apply Approved Class Transfer | Executes a School Board-approved class transfer, updating the student's active class assignment while preserving class-assignment history. | UC-39 Approve or Reject Class Transfer Request |
| UC-40 Submit School Document Request | **UC-41** Submit School Document Request | Allows a Parent to request a supported school certificate/document or submit another administrative inquiry/request for a linked child. | UC-40 Apply Approved Class Transfer |
| UC-41 Review School Document Request | **UC-42** Review School Document Request | Allows Office Staff to verify, request amendment, endorse to the School Board, or reject a submitted school-document or other administrative request. | UC-41 Submit School Document Request |
| UC-42 Issue Requested School Document | **UC-43** Issue Requested School Document | Records direct issuance/completion of a school-document request with official document attachment and reference metadata, and allows authorized users to download the issued document. | UC-42 Review School Document Request |
| UC-43 Track Administrative Request | **UC-44** Track Administrative Request | Displays the current status, review notes, issued results, and chronological status-history timeline of a submitted administrative request. | UC-43 Issue Requested School Document |
| UC-44 Cancel Pending Administrative Request | **UC-45** Cancel Pending Administrative Request | Allows a Parent to cancel or resubmit their own administrative request while it remains in a parent-actionable state. | UC-44 Track Administrative Request |
| UC-45 View Notifications | **UC-46** View Notifications | Displays in-system notifications and live unread badge counts relevant to the signed-in user. | UC-45 Cancel Pending Administrative Request |
| UC-46 Mark Notifications as Read | **UC-47** Mark Notifications as Read | Updates the read status for a single notification or all unread notifications of the signed-in user. | UC-46 View Notifications |
| UC-47 Publish School Announcement | **UC-48** Publish School Announcement | Sends a school notice at once to the active accounts of the school roles, to the accounts of one role, or to the homeroom Teachers and managing Parents of a grade or a class, never to the sender, and shows how many recipients have read each notice. | UC-47 Mark Notifications as Read |
| UC-48 View Role Dashboard | **UC-49** View Role Dashboard | Displays role-specific operational overview cards, linked-children context, and direct navigation shortcuts. | UC-48 Publish School Announcement |
| UC-49 View Student and Class Reports | **UC-50** View Student and Class Reports | Displays school-year class capacity, unassigned student counts, and grade-level roster distribution. | UC-49 View Role Dashboard |
| UC-50 View Attendance Reports | **UC-51** View Attendance Reports | Provides class and school-level attendance summary statistics and daily morning/afternoon attendance matrices. | UC-50 View Student and Class Reports |
| UC-51 View Lunch Service Reports | **UC-52** View Lunch Service Reports | Provides operational and historical lunch-service headcount, meal-type breakdown, and cancellation reports across a selected period. | UC-51 View Attendance Reports |
| UC-52 View Administrative Request Reports | **UC-53** View Administrative Request Reports | Reports administrative request volume and processing-stage statistics across class transfers, document requests, and other inquiries. | UC-52 View Lunch Service Reports |
| UC-53 Manage User Accounts | **UC-54** Manage User Accounts | Creates, updates, activates, and deactivates user accounts. | UC-53 View Administrative Request Reports |
| UC-54 Manage Roles and Permissions | **retired**, no new id | Maintains role-permission assignments used by role-based access control. | UC-54 Manage User Accounts |
| UC-55 Link User Account to Guardian or Staff Profile | **retired**, no new id | Links a login account to the corresponding operational guardian/staff identity. Parent accounts created by Office Staff (UC-14 Create Parent Accounts) are already linked to their guardian record; for them this use case is used only to correct a wrong link (A1). A staff account is never linked to a guardian record (BR-68). | UC-55 View Audit Logs |
| UC-56 Manage Reference Data | **retired**, no new id | Maintains configurable lists used across administrative forms. | UC-56 Publish Class Feed Post |
| UC-57 Configure Notification Templates | **retired**, no new id | Maintains reusable in-system notification text for workflow events. | UC-57 Interact with Class Feed |
| UC-58 View Audit Logs | **UC-55** View Audit Logs | Allows authorized administrators and oversight roles to inspect immutable security and administrative change events. | UC-58 Record Student Periodic Evaluation and Conduct Badges |
| UC-59 Manage System Settings | **retired**, no new id | Maintains school calendar days and daily lunch registration cutoff times. | UC-59 View Student Evaluation and Submit Parent Feedback |
| UC-60 Reset User Password | **retired**, no new id | Allows System Administrator to set a temporary password for a non-administrator account when self-service email recovery cannot be used, forcing password replacement at next login. | nothing: this number is no longer used |
| UC-61 Publish Class Feed Post | **UC-56** Publish Class Feed Post | Allows the Homeroom Teacher to publish, edit, pin/unpin, lock/unlock comments, and delete class feed posts with file attachments (<= 5MB) or external media links. | nothing: this number is no longer used |
| UC-62 Interact with Class Feed | **UC-57** Interact with Class Feed | Allows linked Parents and the Homeroom Teacher to view class feed posts and attachments, toggle reactions, and add or delete comments when enabled. | nothing: this number is no longer used |
| UC-63 Record Student Periodic Evaluation and Conduct Badges | **UC-58** Record Student Periodic Evaluation and Conduct Badges | Allows the Homeroom Teacher to record and update weekly conduct ratings, commendation badges, and qualitative remarks (at most one weekly evaluation per student per week, grade-free, locked for the Teacher when finalized or when its week is over until the Teacher unlocks it, and final once acknowledged by a Parent). | nothing: this number is no longer used |
| UC-64 View Student Evaluation and Submit Parent Feedback | **UC-59** View Student Evaluation and Submit Parent Feedback | Allows a Parent to review weekly conduct evaluations and badges of a linked child, confirm acknowledgement, and submit parent feedback to the Homeroom Teacher. | nothing: this number is no longer used |
| UC-65 Track Official Announcement Acknowledgement | **retired**, no new id | Tracks read receipts and formal acknowledgements from parents or staff for mandatory official school announcements. | nothing: this number is no longer used |
| UC-66 Forgot and Reset Password | **UC-06** Forgot and Reset Password | Lets a non-administrator user set a new password, or set the first password of a Pending Activation account, using a single-use time-limited link sent to the registered email address. | nothing: this number is no longer used |
| UC-67 Create Parent Accounts | **UC-14** Create Parent Accounts | Lets Office Staff create Parent login accounts, one or many at a time, for guardian records that manage a student and have a valid email address and no account; each account is linked to its guardian record and activated by the Parent through an emailed link. | nothing: this number is no longer used |
| UC-68 Review Account Requests | **retired**, no new id | Lets System Administrator approve or reject requested Parent accounts row by row or in bulk; approved accounts are created linked to their guardian record in Pending Activation state. | nothing: this number is no longer used |
| UC-69 Import Class Assignments | **UC-21** Import Class Assignments | Creates the classes of a school year and assigns students to them from a school-provided XLSX workbook made from the provided template. The school year must be in Draft state, and every student in the file must already exist as an active student (UC-08 Create Student Record, UC-10 Import Student Records, BR-10). Placement is decided by the school outside SAWP (BR-70); the result is a Draft school year that is reviewed class by class and then activated (UC-15 Manage School Years, UC-16 Manage Classes, BR-72). | nothing: this number is no longer used |

## The new list, as in Report 3

| New id and name | Old id | Description | Primary actors | Secondary actors | SRS section |
| --- | --- | --- | --- | --- | --- |
| **Authentication & Profile Management** | | | | | |
| UC-01 Login | UC-01 | Authenticates an active user account and directs the signed-in user to the workspace permitted by their assigned role. | Guest | None | 2.1.1 |
| UC-02 View Profile | UC-02 | Displays the signed-in user profile, role badge, account status, and linked guardian or staff profile details relevant to the user role. | All authenticated user roles | None | 2.1.2 |
| UC-03 Update Profile | UC-03 | Allows an authenticated user to update permitted personal profile fields and contact information. | All authenticated user roles | None | 2.1.3 |
| UC-04 Change Password | UC-04 | Allows an authenticated user to change their own account password, including the replacement of the temporary password that the deployment operator sets for a System Administrator account (BR-80). | All authenticated user roles | None | 2.1.4 |
| UC-05 Logout | UC-05 | Ends the current authenticated session and clears client authentication state. | All authenticated user roles | None | 2.1.5 |
| UC-06 Forgot and Reset Password | UC-66 | Lets a non-administrator user set a new password, or set the first password of a Pending Activation account, using a single-use time-limited link sent to the registered email address. | Guest (Non-administrator account holder) | Email Service | 2.1.6 |
| **Student & Guardian Record Management** | | | | | |
| UC-07 View Student Profile | UC-06 | Displays student profile details, class placement, homeroom teacher, and linked guardian information within the viewer's authorized data scope. | Parent, Teacher, Office Staff, School Board | None | 2.2.1 |
| UC-08 Create Student Record | UC-07 | Creates a SAWP record for a student who is already enrolled in the school and activates the record when ready. | Office Staff | None | 2.2.2 |
| UC-09 Update Student Record | UC-08 | Updates permitted administrative information for an existing student record while preserving operational history. | Office Staff | School Board (oversight view) | 2.2.3 |
| UC-10 Import Student Records | UC-09 | Imports new students with their primary guardian, and updates existing students and their primary guardian, from school-provided Excel (.xlsx) templates, each in its own dialog, without creating login accounts. | Office Staff | None | 2.2.4 |
| UC-11 Link or Unlink Guardian to Student | UC-10 | Maintains the relationship between a student record and one or more Parent profiles, including primary contact designation. | Office Staff | Parent | 2.2.5 |
| UC-12 Update Contact Information | UC-11 | Updates guardian contact details (phone number, address, relationship, and school-managed email updates) used for home-school communication. | Parent, Office Staff | Email Service (email verification link) | 2.2.6 |
| UC-13 View Student Administrative History | UC-12 | Shows the administrative history of a student in one tab of the student detail: class assignments, attendance counts, recent requests and lunch registrations, and for school staff the changes made to the student record. | Office Staff, School Board, Teacher, Parent | None | 2.2.7 |
| UC-14 Create Parent Accounts | UC-67 | Lets Office Staff create Parent login accounts, one or many at a time, for guardian records that manage a student and have a valid email address and no account; each account is linked to its guardian record and activated by the Parent through an emailed link. | Office Staff | Email Service | 2.2.8 |
| **School Year & Class Management** | | | | | |
| UC-15 Manage School Years | UC-13 | Creates, activates, updates, and archives school-year records. A new school year starts in Draft state; its classes and class assignments are set up, normally by import (UC-21 Import Class Assignments), reviewed class by class (UC-16 Manage Classes), and the year is then activated (BR-72). | Office Staff | None | 2.3.1 |
| UC-16 Manage Classes | UC-14 | Creates and maintains classes for a school year, and marks each class of a Draft school year as reviewed before the year is activated (UC-15 Manage School Years, BR-72). Classes are created by import (UC-21 Import Class Assignments) or manually. | Office Staff | None | 2.3.2 |
| UC-17 Assign Teacher | UC-15 | Assigns the homeroom Teacher of a class, replaces or removes them; a change takes effect at once. | Office Staff | Teacher | 2.3.3 |
| UC-18 Assign Students to Class | UC-16 | Assigns one or more active students to a class in the selected school year. | Office Staff | None | 2.3.4 |
| UC-19 View Class Roster | UC-17 | Displays the current student roster, gender/boarding summary, and primary guardian contact details for an authorized class or homeroom class. | Teacher, Office Staff, School Board | None | 2.3.5 |
| UC-20 Manage School Calendar | UC-20 | Maintains official school days, holidays, and makeup school days across single dates or date ranges for attendance and lunch validation. | Office Staff | None | 2.3.6 |
| UC-21 Import Class Assignments | UC-69 | Creates the classes of a school year and assigns students to them from a school-provided XLSX workbook made from the provided template. The school year must be in Draft state, and every student in the file must already exist as an active student (UC-08 Create Student Record, UC-10 Import Student Records, BR-10). Placement is decided by the school outside SAWP (BR-70); the result is a Draft school year that is reviewed class by class and then activated (UC-15 Manage School Years, UC-16 Manage Classes, BR-72). | Office Staff | None | 2.3.7 |
| **Attendance & Leave Management** | | | | | |
| UC-22 Record Daily Attendance | UC-21 | Records the morning or afternoon attendance of the students in the Teacher’s assigned class. A Morning excused absence recorded before the kitchen cutoff cancels the student’s lunch meal of the day. | Teacher | Service Staff (receive the updated meal count) | 2.4.1 |
| UC-23 Edit Attendance Record | UC-22 | Office Staff correct a locked attendance record, or fill in the attendance of a past school day that has no submitted sheet, always with a reason. They can also unlock the sheet of a past school day so that the homeroom Teacher saves it again. | Office Staff | None | 2.4.2 |
| UC-24 View Class Attendance | UC-23 | Displays the attendance sheet and counts of an authorized class. The Teacher records contact notes for unexcused absences and asks Office Staff to unlock a locked sheet; Office Staff can view the list of unexcused absences that have no contact note yet. | Teacher, Office Staff, School Board | None | 2.4.3 |
| UC-25 View Child Attendance | UC-24 | Allows a Parent to review monthly and daily attendance status, session details, and summary counts for a linked child. | Parent | None | 2.4.4 |
| UC-26 Submit Leave or Absence Request | UC-25 | Allows a Parent to submit, edit/resubmit, cancel, or withdraw a leave request with session selection, meal-retention option, and supporting attachments for a linked child. | Parent | Teacher, School Board, Service Staff | 2.4.5 |
| UC-27 Review Routine Leave Request | UC-26 | Allows the Teacher to review routine absence requests for their class. | Teacher | School Board | 2.4.6 |
| UC-28 Approve or Reject Escalated Leave Request | UC-27 | Handles leave requests requiring higher-level authorization. | School Board | Teacher | 2.4.7 |
| UC-29 Generate Attendance Summary | UC-28 | Produces operational attendance summaries and daily attendance matrices by class and date range. | Teacher, Office Staff, School Board | None | 2.4.8 |
| **School Lunch Service Management** | | | | | |
| UC-30 Register Child for Lunch | UC-29 | Registers a linked child for school lunch on one or more open service dates before the daily cutoff. Every registered student receives the menu served that day (BR-75). | Parent | Service Staff | 2.5.1 |
| UC-31 Cancel Lunch Registration | UC-30 | Cancels a linked child's active daily lunch registration before the configured cutoff time. | Parent | Service Staff | 2.5.2 |
| UC-32 View Child Lunch Calendar | UC-31 | Displays a linked child's monthly lunch-service calendar, daily menu, cutoff times, and registration/cancellation statuses. | Parent | None | 2.5.3 |
| UC-33 Manage Lunch Service Days | UC-32 | Configures lunch service availability, cutoff times, and daily menus, and locks or unlocks daily meal counts for kitchen operations. | Service Staff | Parent (closure and earlier-cutoff notices) | 2.5.4 |
| UC-34 View Daily Meal List and Count | UC-33 | Provides Service Staff and authorized staff with the live daily meal headcount board, class breakdown, and student-level meal list needed for kitchen operations. | Service Staff, Teacher (Homeroom Boarding View), Office Staff, School Board | None | 2.5.5 |
| UC-35 Adjust Lunch Registration | UC-34 | Allows Service Staff to inspect meal-change logs and restore a cancelled meal registration (including exceptional post-cutoff restoration with mandatory reason). | Service Staff | Parent | 2.5.6 |
| UC-36 Generate Lunch Service Summary | UC-35 | Produces daily class-by-class and period-based lunch-registration and meal-count summaries for kitchen operations and school oversight. | Service Staff, Office Staff, School Board | None | 2.5.7 |
| **Administrative Requests & School Documents** | | | | | |
| UC-37 Submit Class Transfer Request | UC-36 | Allows a Parent to request that a linked child be moved to another class within the same grade. | Parent | Office Staff, School Board | 2.6.1 |
| UC-38 Review Class Transfer Request | UC-37 | Allows Office Staff to verify, request amendment, endorse to the School Board, or reject a submitted class-transfer request. | Office Staff | School Board, Parent | 2.6.2 |
| UC-39 Approve or Reject Class Transfer Request | UC-38 | Allows the School Board to approve or reject an endorsed class-transfer request (and other Board-level administrative requests). | School Board | Office Staff, Parent | 2.6.3 |
| UC-40 Apply Approved Class Transfer | UC-39 | Executes a School Board-approved class transfer, updating the student's active class assignment while preserving class-assignment history. | Office Staff | Parent, Teacher | 2.6.4 |
| UC-41 Submit School Document Request | UC-40 | Allows a Parent to request a supported school certificate/document or submit another administrative inquiry/request for a linked child. | Parent | Office Staff, School Board | 2.6.5 |
| UC-42 Review School Document Request | UC-41 | Allows Office Staff to verify, request amendment, endorse to the School Board, or reject a submitted school-document or other administrative request. | Office Staff | School Board, Parent | 2.6.6 |
| UC-43 Issue Requested School Document | UC-42 | Records direct issuance/completion of a school-document request with official document attachment and reference metadata, and allows authorized users to download the issued document. | Office Staff, Parent (Download Issued Document) | School Board | 2.6.7 |
| UC-44 Track Administrative Request | UC-43 | Displays the current status, review notes, issued results, and chronological status-history timeline of a submitted administrative request. | Parent, Office Staff, School Board | None | 2.6.8 |
| UC-45 Cancel Pending Administrative Request | UC-44 | Allows a Parent to cancel or resubmit their own administrative request while it remains in a parent-actionable state. | Parent | Office Staff | 2.6.9 |
| **Notifications & Announcements** | | | | | |
| UC-46 View Notifications | UC-45 | Displays in-system notifications and live unread badge counts relevant to the signed-in user. | All authenticated user roles | None | 2.7.1 |
| UC-47 Mark Notifications as Read | UC-46 | Updates the read status for a single notification or all unread notifications of the signed-in user. | All authenticated user roles | None | 2.7.2 |
| UC-48 Publish School Announcement | UC-47 | Sends a school notice at once to the active accounts of the school roles, to the accounts of one role, or to the homeroom Teachers and managing Parents of a grade or a class, never to the sender, and shows how many recipients have read each notice. | Office Staff, School Board | None | 2.7.3 |
| **Operational Dashboards & Reports** | | | | | |
| UC-49 View Role Dashboard | UC-48 | Displays role-specific operational overview cards, linked-children context, and direct navigation shortcuts. | All authenticated user roles | None | 2.8.1 |
| UC-50 View Student and Class Reports | UC-49 | Displays school-year class capacity, unassigned student counts, and grade-level roster distribution. | Office Staff, School Board | None | 2.8.2 |
| UC-51 View Attendance Reports | UC-50 | Provides class and school-level attendance summary statistics and daily morning/afternoon attendance matrices. | Teacher, Office Staff, School Board | None | 2.8.3 |
| UC-52 View Lunch Service Reports | UC-51 | Provides operational and historical lunch-service headcount, meal-type breakdown, and cancellation reports across a selected period. | Service Staff, Office Staff, School Board | None | 2.8.4 |
| UC-53 View Administrative Request Reports | UC-52 | Reports administrative request volume and processing-stage statistics across class transfers, document requests, and other inquiries. | Office Staff, School Board | None | 2.8.5 |
| **System Administration & Audit** | | | | | |
| UC-54 Manage User Accounts | UC-53 | Creates, updates, activates, and deactivates user accounts. | System Administrator | School Board (read-only staff list, A7) | 2.9.1 |
| UC-55 View Audit Logs | UC-58 | Allows authorized administrators and oversight roles to inspect immutable security and administrative change events. | System Administrator, Office Staff, School Board | None | 2.9.2 |
| **Home-School Communication & Contact Book** | | | | | |
| UC-56 Publish Class Feed Post | UC-61 | Allows the Homeroom Teacher to publish, edit, pin/unpin, lock/unlock comments, and delete class feed posts with file attachments (<= 5MB) or external media links. | Teacher (Homeroom Teacher) | Parent | 2.10.1 |
| UC-57 Interact with Class Feed | UC-62 | Allows linked Parents and the Homeroom Teacher to view class feed posts and attachments, toggle reactions, and add or delete comments when enabled. | Parent, Teacher (Homeroom Teacher) | Office Staff and School Board (read only, A3) | 2.10.2 |
| UC-58 Record Student Periodic Evaluation and Conduct Badges | UC-63 | Allows the Homeroom Teacher to record and update weekly conduct ratings, commendation badges, and qualitative remarks (at most one weekly evaluation per student per week, grade-free, locked for the Teacher when finalized or when its week is over until the Teacher unlocks it, and final once acknowledged by a Parent). | Teacher (Homeroom Teacher) | Parent, Office Staff and School Board (read only, A5) | 2.10.3 |
| UC-59 View Student Evaluation and Submit Parent Feedback | UC-64 | Allows a Parent to review weekly conduct evaluations and badges of a linked child, confirm acknowledgement, and submit parent feedback to the Homeroom Teacher. | Parent | Teacher | 2.10.4 |

## Retired use cases: no new id

| Old id and name | What it was | Actors | Why it is gone, and what to use instead |
| --- | --- | --- | --- |
| UC-18 Manage Class Schedule | Creates and updates the weekly schedule for a class. | Office Staff | Retired 09/12/2026: SAWP keeps no class timetables; the timetable is a pinned class feed post (Section 4.3). |
| UC-19 View Child or Class Schedule | Displays the current class schedule to Parent and school staff. | Parent, Teacher | Retired 09/12/2026: SAWP keeps no class timetables (Section 4.3). |
| UC-54 Manage Roles and Permissions | Maintains role-permission assignments used by role-based access control. | System Administrator | Retired 14/12/2026: access is decided by the role of the account (BR-05, BR-73); permissions are not set per role. |
| UC-55 Link User Account to Guardian or Staff Profile | Links a login account to the corresponding operational guardian/staff identity. Parent accounts created by Office Staff (UC-14 Create Parent Accounts) are already linked to their guardian record; for them this use case is used only to correct a wrong link (A1). A staff account is never linked to a guardian record (BR-68). | System Administrator | Retired 10/12/2026: every account is linked to its guardian record or staff profile when it is created (BR-47). |
| UC-56 Manage Reference Data | Maintains configurable lists used across administrative forms. | System Administrator | Retired 09/12/2026: the document types and other lists are fixed in SAWP (Section 4.3). |
| UC-57 Configure Notification Templates | Maintains reusable in-system notification text for workflow events. | System Administrator | Retired 09/12/2026: application messages are fixed texts (Section 4.2). |
| UC-59 Manage System Settings | Maintains school calendar days and daily lunch registration cutoff times. | System Administrator (lunch cutoff and service days), Office Staff (School Calendar) | Retired 10/12/2026: the school calendar is UC-20 Manage School Calendar and the lunch cutoff UC-33 Manage Lunch Service Days; deployment settings have no screen (Section 3.2.5). |
| UC-60 Reset User Password | Allows System Administrator to set a temporary password for a non-administrator account when self-service email recovery cannot be used, forcing password replacement at next login. | System Administrator | Retired 09/12/2026: SAWP issues no temporary passwords; users reset a password by emailed link (UC-06 Forgot and Reset Password). |
| UC-65 Track Official Announcement Acknowledgement | Tracks read receipts and formal acknowledgements from parents or staff for mandatory official school announcements. | Office Staff, School Board | Retired 09/12/2026: school notices show how many recipients have read them instead (UC-48 Publish School Announcement). |
| UC-68 Review Account Requests | Lets System Administrator approve or reject requested Parent accounts row by row or in bulk; approved accounts are created linked to their guardian record in Pending Activation state. | System Administrator | Retired 08/12/2026: Office Staff create Parent accounts directly (UC-14 Create Parent Accounts). |
