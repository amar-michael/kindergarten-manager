using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Data;

/// <summary>
/// The connection to SQL Server through Entity Framework Core (EF Core).
/// Each DbSet is a table; LINQ queries on it are translated to SQL.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<SchoolYearRecord> SchoolYears => Set<SchoolYearRecord>();
    public DbSet<Kindergarten> Kindergartens => Set<Kindergarten>();
    public DbSet<KindergartenSchoolYear> KindergartenSchoolYears => Set<KindergartenSchoolYear>();
    public DbSet<Family> Families => Set<Family>();
    public DbSet<Parent> Parents => Set<Parent>();
    public DbSet<Child> Children => Set<Child>();
    public DbSet<ChildSchoolYear> ChildSchoolYears => Set<ChildSchoolYear>();
    public DbSet<FormTemplateRecord> FormTemplates => Set<FormTemplateRecord>();
    public DbSet<RegistrationForm> RegistrationForms => Set<RegistrationForm>();
    public DbSet<Inquiry> Inquiries => Set<Inquiry>();
    public DbSet<AuthorizedPickup> AuthorizedPickups => Set<AuthorizedPickup>();
    public DbSet<ChildExtendedDay> ChildExtendedDays => Set<ChildExtendedDay>();
    public DbSet<LatePickupOption> LatePickupOptions => Set<LatePickupOption>();
    public DbSet<KindergartenDayHours> KindergartenHours => Set<KindergartenDayHours>();
    public DbSet<LatePickup> LatePickups => Set<LatePickup>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeKindergarten> EmployeeKindergartens => Set<EmployeeKindergarten>();
    public DbSet<WorkShift> WorkShifts => Set<WorkShift>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<OperatorProfile> OperatorProfile => Set<OperatorProfile>();
    public DbSet<Calendar> Calendars => Set<Calendar>();
    public DbSet<KindergartenStaffMember> KindergartenStaff => Set<KindergartenStaffMember>();
    public DbSet<CalendarEvent> CalendarEvents => Set<CalendarEvent>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        // Only what EF Core cannot guess from the names is configured here.
        model.Entity<SchoolYearRecord>().ToTable("SchoolYears");
        model.Entity<FormTemplateRecord>().ToTable("FormTemplates");
        model.Entity<RegistrationForm>().HasKey(f => f.Id);
        model.Entity<RegistrationForm>().HasOne(f => f.ReplacedBy).WithMany().HasForeignKey(f => f.ReplacedByFormId);
        model.Entity<Kindergarten>().Property(k => k.OperatorNationalId).IsFixedLength();
        model.Entity<KindergartenStaffMember>().ToTable("KindergartenStaff").Property(s => s.Share).HasPrecision(3, 2);
        model.Entity<OperatorProfile>().ToTable("OperatorProfile").Property(o => o.Id).ValueGeneratedNever();
        model.Entity<OperatorProfile>().Property(o => o.NationalId).IsFixedLength();
        model.Entity<RegistrationForm>().Property(f => f.OperatorNationalId).IsFixedLength();
        model.Entity<Calendar>().Property(c => c.ApprovedHash).IsFixedLength();
        model.Entity<Calendar>().HasMany(c => c.Events).WithOne(e => e.Calendar).HasForeignKey(e => e.CalendarId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<Child>().HasMany(c => c.Pickups).WithOne().HasForeignKey(p => p.ChildId);
        model.Entity<Inquiry>().HasOne(i => i.Form).WithOne(f => f.Inquiry).HasForeignKey<RegistrationForm>(f => f.InquiryId);
        model.Entity<Inquiry>().Property(i => i.CreatedAt).ValueGeneratedOnAdd();
        model.Entity<Inquiry>().HasOne(i => i.Registration).WithMany().HasForeignKey(i => i.ChildSchoolYearId);
        model.Entity<RegistrationForm>().Property(f => f.TokenHash).IsFixedLength();
        model.Entity<RegistrationForm>().Property(f => f.ContentHash).IsFixedLength();
        model.Entity<RegistrationForm>().Property(f => f.SignerNationalId).IsFixedLength();
        model.Entity<ChildSchoolYear>().HasOne(r => r.Form).WithOne(f => f.Registration).HasForeignKey<RegistrationForm>(f => f.ChildSchoolYearId);
        model.Entity<KindergartenSchoolYear>().HasKey(k => new { k.KindergartenId, k.SchoolYearId });
        model.Entity<KindergartenSchoolYear>().HasOne(k => k.SchoolYear).WithMany().HasForeignKey(k => k.SchoolYearId);
        model.Entity<Kindergarten>().HasMany(k => k.SchoolYears).WithOne().HasForeignKey(k => k.KindergartenId);
        model.Entity<ChildSchoolYear>().ToTable("ChildSchoolYears")
            .HasOne(p => p.SchoolYear).WithMany().HasForeignKey(p => p.SchoolYearId);
        model.Entity<KindergartenDayHours>().ToTable("KindergartenHours");
        model.Entity<ChildExtendedDay>()
            .HasOne(e => e.LatePickupOption).WithMany().HasForeignKey(e => e.LatePickupOptionId);

        model.Entity<Child>(child =>
        {
            child.HasOne(c => c.Family).WithMany(f => f.Children).HasForeignKey(c => c.FamilyId);
            child.HasOne(c => c.Kindergarten).WithMany(k => k.Children).HasForeignKey(c => c.KindergartenId);
            child.HasMany(c => c.Registrations).WithOne(r => r.Child).HasForeignKey(r => r.ChildId);
            child.HasMany(c => c.ExtendedDays).WithOne().HasForeignKey(e => e.ChildId);
            child.HasMany(c => c.LatePickups).WithOne().HasForeignKey(l => l.ChildId);
        });

        model.Entity<Employee>()
            .HasMany(e => e.Kindergartens).WithOne().HasForeignKey(ek => ek.EmployeeId);

        // The scripts define CHAR(9) and DECIMAL(10,2); telling EF Core keeps
        // its parameters the same type, so SQL Server can use the indexes.
        model.Entity<Child>().Property(c => c.NationalId).HasColumnType("char(9)");
        model.Entity<Parent>().Property(p => p.NationalId).HasColumnType("char(9)");
        model.Entity<Employee>().Property(e => e.NationalId).HasColumnType("char(9)");
        foreach (var property in model.Model.GetEntityTypes()
                     .SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            property.SetColumnType(property.Name == "AdaptationHours" ? "decimal(5,2)" : "decimal(10,2)");
        }
    }
}
