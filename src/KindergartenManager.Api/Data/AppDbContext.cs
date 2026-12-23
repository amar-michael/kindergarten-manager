using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Data;

/// <summary>
/// The connection to SQL Server through Entity Framework Core (EF Core).
/// Each DbSet is a table; LINQ queries on it are translated to SQL.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Kindergarten> Kindergartens => Set<Kindergarten>();
    public DbSet<Family> Families => Set<Family>();
    public DbSet<Parent> Parents => Set<Parent>();
    public DbSet<Child> Children => Set<Child>();
    public DbSet<ChildPricing> PricingAgreements => Set<ChildPricing>();
    public DbSet<ChildExtendedDay> ChildExtendedDays => Set<ChildExtendedDay>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeKindergarten> EmployeeKindergartens => Set<EmployeeKindergarten>();
    public DbSet<WorkShift> WorkShifts => Set<WorkShift>();
    public DbSet<Setting> Settings => Set<Setting>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        // Only what EF Core cannot guess from the names is configured here.
        model.Entity<ChildPricing>().ToTable("PricingAgreements");

        model.Entity<Child>(child =>
        {
            child.HasOne(c => c.Family).WithMany(f => f.Children).HasForeignKey(c => c.FamilyId);
            child.HasOne(c => c.Kindergarten).WithMany(k => k.Children).HasForeignKey(c => c.KindergartenId);
            child.HasMany(c => c.PricingAgreements).WithOne().HasForeignKey(p => p.ChildId);
            child.HasMany(c => c.ExtendedDays).WithOne().HasForeignKey(e => e.ChildId);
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
