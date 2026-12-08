namespace Core.Constants;

// Every audit log action name. Format: UPPER_SNAKE_CASE, business object first, then the verb
// in present tense (e.g. CLASS_CREATE, LEAVE_REQUEST_APPROVE). Write audit entries only through
// IAuditService.LogActionAsync with one of these constants; never use a string literal.
public static class AuditActions
{
    // Users and system settings (System Administrator)
    public const string UserCreate = "USER_CREATE";
    public const string UserDelete = "USER_DELETE";
    public const string UserUpdateRoles = "USER_UPDATE_ROLES";
    public const string UserActivate = "USER_ACTIVATE";
    public const string UserDeactivate = "USER_DEACTIVATE";
    public const string UserResetPassword = "USER_RESET_PASSWORD";
    public const string UserChangePassword = "USER_CHANGE_PASSWORD";
    public const string UserChangePasswordFailed = "USER_CHANGE_PASSWORD_FAILED"; // refused own password change; reason in the new values
    public const string UserRecoverPassword = "USER_RECOVER_PASSWORD"; // new password set through an emailed link (UC-66)
    public const string UserActivateByLink = "USER_ACTIVATE_BY_LINK"; // first password set through the activation link (UC-66 A3)
    public const string UserActivationLinkSent = "USER_ACTIVATION_LINK_SENT";
    public const string UserPasswordLinkRequest = "USER_PASSWORD_LINK_REQUEST"; // "forgot password" form sent (UC-66); result in the new values
    public const string UserLinkRejected = "USER_LINK_REJECTED"; // an activation, recovery or email-change link that cannot be used (MSG57)
    public const string UserLogin = "USER_LOGIN";
    public const string UserLoginFailed = "USER_LOGIN_FAILED"; // refused sign-in; the reason is in the new values
    public const string UserLogout = "USER_LOGOUT";
    public const string UserChangeEmail = "USER_CHANGE_EMAIL";
    public const string EmailChangeRequestSubmit = "EMAIL_CHANGE_REQUEST_SUBMIT";
    public const string EmailChangeRequestDecide = "EMAIL_CHANGE_REQUEST_DECIDE";
    public const string SchoolCalendarDayConfigure = "SCHOOL_CALENDAR_DAY_CONFIGURE";

    // School years and classes
    public const string SchoolYearCreate = "SCHOOL_YEAR_CREATE";
    public const string SchoolYearActivate = "SCHOOL_YEAR_ACTIVATE";
    public const string SchoolYearDelete = "SCHOOL_YEAR_DELETE";
    public const string ClassCreate = "CLASS_CREATE";
    public const string ClassUpdate = "CLASS_UPDATE";
    public const string ClassAssignHomeroomTeacher = "CLASS_ASSIGN_HOMEROOM_TEACHER";
    public const string ClassUnassignHomeroomTeacher = "CLASS_UNASSIGN_HOMEROOM_TEACHER";
    public const string ClassAssignStudents = "CLASS_ASSIGN_STUDENTS";
    public const string ClassRemoveStudent = "CLASS_REMOVE_STUDENT";
    public const string ClassDelete = "CLASS_DELETE";
    public const string ClassImportAssignments = "CLASS_IMPORT_ASSIGNMENTS";
    public const string ClassMarkReviewed = "CLASS_MARK_REVIEWED";

    // Students
    public const string StudentCreate = "STUDENT_CREATE";
    public const string StudentUpdate = "STUDENT_UPDATE";
    public const string StudentActivate = "STUDENT_ACTIVATE";
    public const string StudentResolveDuplicate = "STUDENT_RESOLVE_DUPLICATE";
    public const string StudentBulkImport = "STUDENT_BULK_IMPORT";
    public const string StaffBulkImport = "STAFF_BULK_IMPORT"; // staff accounts created from an import file
    public const string StudentGuardianLink = "STUDENT_GUARDIAN_LINK";
    public const string StudentGuardianUpdate = "STUDENT_GUARDIAN_UPDATE";
    public const string StudentGuardianUnlink = "STUDENT_GUARDIAN_UNLINK";
    public const string GuardianContactUpdate = "GUARDIAN_CONTACT_UPDATE";
    public const string AccountRequestSaveDraft = "ACCOUNT_REQUEST_SAVE_DRAFT";
    public const string AccountRequestSubmit = "ACCOUNT_REQUEST_SUBMIT";
    public const string AccountRequestDecide = "ACCOUNT_REQUEST_DECIDE";
    public const string AccountRequestCloseRows = "ACCOUNT_REQUEST_CLOSE_ROWS";
    public const string AccountRequestResubmit = "ACCOUNT_REQUEST_RESUBMIT";
    public const string AccountRequestResendActivation = "ACCOUNT_REQUEST_RESEND_ACTIVATION";

    // Attendance
    public const string AttendanceSubmit = "ATTENDANCE_SUBMIT";
    public const string AttendanceUpdate = "ATTENDANCE_UPDATE";
    public const string AttendanceCorrect = "ATTENDANCE_CORRECT";
    public const string AttendanceContactNoteCreate = "ATTENDANCE_CONTACT_NOTE_CREATE";
    public const string AttendanceContactNoteSupersede = "ATTENDANCE_CONTACT_NOTE_SUPERSEDE";
    public const string AttendanceReattendanceRequest = "ATTENDANCE_REATTENDANCE_REQUEST";
    public const string AttendanceSheetUnlock = "ATTENDANCE_SHEET_UNLOCK";
    public const string AttendanceSheetLock = "ATTENDANCE_SHEET_LOCK";
    public const string AttendanceReattendanceReject = "ATTENDANCE_REATTENDANCE_REJECT";

    // Requests
    public const string LeaveRequestSubmit = "LEAVE_REQUEST_SUBMIT";
    public const string LeaveRequestForward = "LEAVE_REQUEST_FORWARD";
    public const string LeaveRequestApprove = "LEAVE_REQUEST_APPROVE";
    public const string LeaveRequestReject = "LEAVE_REQUEST_REJECT";
    public const string LeaveRequestCancel = "LEAVE_REQUEST_CANCEL";
    public const string LeaveRequestRequestMoreInfo = "LEAVE_REQUEST_REQUEST_MORE_INFO";
    public const string LeaveRequestResubmit = "LEAVE_REQUEST_RESUBMIT";
    public const string LeaveRequestWithdraw = "LEAVE_REQUEST_WITHDRAW";
    public const string ClassTransferRequestExecute = "CLASS_TRANSFER_REQUEST_EXECUTE";
    public const string AdministrativeRequestSubmit = "ADMINISTRATIVE_REQUEST_SUBMIT";
    public const string AdministrativeRequestAmendment = "ADMINISTRATIVE_REQUEST_AMENDMENT";
    public const string AdministrativeRequestResubmit = "ADMINISTRATIVE_REQUEST_RESUBMIT";
    public const string AdministrativeRequestEndorse = "ADMINISTRATIVE_REQUEST_ENDORSE";
    public const string AdministrativeRequestDirectIssue = "ADMINISTRATIVE_REQUEST_DIRECT_ISSUE";
    public const string AdministrativeRequestBoardReturn = "ADMINISTRATIVE_REQUEST_BOARD_RETURN";
    public const string AdministrativeRequestApprove = "ADMINISTRATIVE_REQUEST_APPROVE";
    public const string AdministrativeRequestReject = "ADMINISTRATIVE_REQUEST_REJECT";
    public const string AdministrativeRequestCancel = "ADMINISTRATIVE_REQUEST_CANCEL";

    // Lunch and boarding
    public const string LunchServiceDayConfigure = "LUNCH_SERVICE_DAY_CONFIGURE";
    public const string LunchServiceDayConfigureCutoff = "LUNCH_SERVICE_DAY_CONFIGURE_CUTOFF";
    public const string LunchServiceDayLock = "LUNCH_SERVICE_DAY_LOCK";
    public const string LunchServiceDayUnlock = "LUNCH_SERVICE_DAY_UNLOCK";
    public const string LunchMealRestore = "LUNCH_MEAL_RESTORE";
    public const string LunchRegistrationWaitlist = "LUNCH_REGISTRATION_WAITLIST";
    // Old entries only: meal types were removed (one standard lunch). Kept so the audit log still names old rows.
    public const string LunchRegistrationUpdateMealType = "LUNCH_REGISTRATION_UPDATE_MEAL_TYPE";
    public const string LunchMonthlyQuotaConfigure = "LUNCH_MONTHLY_QUOTA_CONFIGURE";
    public const string LunchMonthlyQuotaClear = "LUNCH_MONTHLY_QUOTA_CLEAR";
    public const string LunchDishCreate = "LUNCH_DISH_CREATE";
    public const string LunchDishUpdate = "LUNCH_DISH_UPDATE";
    public const string LunchDishDelete = "LUNCH_DISH_DELETE";
    public const string LunchMenuTemplateCreate = "LUNCH_MENU_TEMPLATE_CREATE";
    public const string LunchMenuTemplateUpdate = "LUNCH_MENU_TEMPLATE_UPDATE";
    public const string LunchMenuTemplateDelete = "LUNCH_MENU_TEMPLATE_DELETE";
    public const string LunchMenuTemplateApply = "LUNCH_MENU_TEMPLATE_APPLY";
    // Old entries only: student meal profiles were removed (one standard lunch). Kept so the audit log still names old rows.
    public const string StudentMealProfileUpdate = "STUDENT_MEAL_PROFILE_UPDATE";
    public const string BoardingIncidentCreate = "BOARDING_INCIDENT_CREATE";

    // E-contact book & broadcasts
    public const string PostCommentDelete = "POST_COMMENT_DELETE";
    public const string SchoolBroadcastSend = "SCHOOL_BROADCAST_SEND";

    // Admin configuration (UC-54..UC-57)
    public const string RolePermissionsUpdate = "ROLE_PERMISSIONS_UPDATE";
    public const string UserProfileLinkUpdate = "USER_PROFILE_LINK_UPDATE";
    public const string ReferenceItemSave = "REFERENCE_ITEM_SAVE";
    public const string NotificationTemplateSave = "NOTIFICATION_TEMPLATE_SAVE";
}
