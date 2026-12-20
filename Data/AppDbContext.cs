using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SignSakay.Models;

namespace SignSakay.Data;

/// <summary>Entity Framework Core context. The Identity tables hold the admin accounts.</summary>
public class AppDbContext : IdentityDbContext<IdentityUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Stop> Stops => Set<Stop>();
    public DbSet<JeepneyRoute> Routes => Set<JeepneyRoute>();
    public DbSet<RouteStop> RouteStops => Set<RouteStop>();
    public DbSet<RouteSegment> RouteSegments => Set<RouteSegment>();
    public DbSet<SignboardAlias> SignboardAliases => Set<SignboardAlias>();
    public DbSet<Landmark> Landmarks => Set<Landmark>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Stop>().HasIndex(s => s.Code).IsUnique();
        b.Entity<JeepneyRoute>().HasIndex(r => r.Code).IsUnique();
        b.Entity<RouteStop>().HasIndex(rs => new { rs.RouteId, rs.SequenceNo }).IsUnique();
        b.Entity<RouteStop>().HasOne(rs => rs.Stop).WithMany().OnDelete(DeleteBehavior.Restrict);
        b.Entity<SignboardAlias>().HasIndex(a => new { a.RouteId, a.NormalizedText, a.Direction }).IsUnique();
    }
}
