using Meldeplattform.Application.Persistence;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace Meldeplattform.Infrastructure.Persistence;

public sealed class ApplicationDbContext : IdentityDbContext<
    ApplicationUser,
    IdentityRole<Guid>,
    Guid,
    IdentityUserClaim<Guid>,
    IdentityUserRole<Guid>,
    IdentityUserLogin<Guid>,
    IdentityRoleClaim<Guid>,
    IdentityUserToken<Guid>,
    IdentityUserPasskey<Guid>>, IUnitOfWork
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Report> Reports => Set<Report>();
    public DbSet<UploadedFile> UploadedFiles => Set<UploadedFile>();
    public DbSet<Result> Results => Set<Result>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<ReporterGroup> ReporterGroups => Set<ReporterGroup>();
    public DbSet<ReporterGroupMembership> ReporterGroupMemberships => Set<ReporterGroupMembership>();
    public DbSet<Survey> Surveys => Set<Survey>();
    public DbSet<SurveyParticipant> SurveyParticipants => Set<SurveyParticipant>();
    public DbSet<InvitationGroupSelection> InvitationGroupSelections => Set<InvitationGroupSelection>();
    public DbSet<InvitationSurveySelection> InvitationSurveySelections => Set<InvitationSurveySelection>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<IdentityUserPasskey<Guid>>(passkey =>
        {
            passkey.ToTable("AspNetUserPasskeys");
            passkey.HasKey(item => item.CredentialId);
            passkey.Property(item => item.CredentialId).IsRequired();
            passkey.Property(item => item.UserId).IsRequired();

            passkey.OwnsOne(item => item.Data, data =>
            {
                data.Property(item => item.PublicKey).IsRequired();
                data.Property(item => item.Name).IsRequired();
                data.Property(item => item.CreatedAt).IsRequired();
                data.Property(item => item.SignCount).IsRequired();
                data.Property(item => item.Transports).IsRequired();
                data.Property(item => item.IsUserVerified).IsRequired();
                data.Property(item => item.IsBackupEligible).IsRequired();
                data.Property(item => item.IsBackedUp).IsRequired();
                data.Property(item => item.AttestationObject).IsRequired();
                data.Property(item => item.ClientDataJson).IsRequired();
            });

            passkey.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(item => item.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RejectAuditMutations();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        RejectAuditMutations();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        RejectAuditMutations();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void RejectAuditMutations()
    {
        var mutatedAuditEvent = ChangeTracker.Entries<AuditEvent>()
            .Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted);
        if (mutatedAuditEvent)
        {
            throw new InvalidOperationException("Audit events are append-only.");
        }
    }
}
