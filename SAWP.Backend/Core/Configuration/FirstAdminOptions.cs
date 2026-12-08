namespace Core.Configuration;

// First Admin account, created on startup only while no Admin account exists (e.g. a new
// production database). Supply the password through an environment variable or a secret store,
// never a committed file, and remove it once the account exists.
public class FirstAdminOptions
{
    public const string SectionName = "Seed:Admin";
    public string? Email { get; set; }
    // Used when Seed:Admin:FullName is not set; it passes the person-name rules (OVR-16, OVR-17) like any other name.
    public const string DefaultFullName = "Quản Trị Viên Hệ Thống";

    public string FullName { get; set; } = DefaultFullName;
    public string? Password { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Email) ||
        !string.IsNullOrWhiteSpace(Password);
}
