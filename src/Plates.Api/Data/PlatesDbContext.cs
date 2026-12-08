using System.Linq.Expressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Plates.Api.Accounts;

namespace Plates.Api.Data;

public class PlatesDbContext(DbContextOptions<PlatesDbContext> options, GymContext gymContext)
    : IdentityDbContext<User, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Gym> Gyms => Set<Gym>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    public DbSet<Exercise> Exercises => Set<Exercise>();

    public DbSet<TrainingProgram> Programs => Set<TrainingProgram>();

    public DbSet<TrainingProgramExercise> ProgramExercises => Set<TrainingProgramExercise>();

    public DbSet<ClientExerciseState> ExerciseStates => Set<ClientExerciseState>();

    public DbSet<Workout> Workouts => Set<Workout>();

    public DbSet<WorkoutExercise> WorkoutExercises => Set<WorkoutExercise>();

    public DbSet<WorkoutSet> WorkoutSets => Set<WorkoutSet>();

    /// <summary>Every weight and Record column, in kg: <c>numeric(5,1)</c>, one decimal place.</summary>
    private const int WeightPrecision = 5;

    private const int WeightScale = 1;

    /// <summary>The Gym every gym-owned query is filtered by; null matches no gym-owned row.</summary>
    private Guid? CurrentTenantId => gymContext.TenantId;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Gym>(gym =>
        {
            gym.Property(g => g.Name).HasMaxLength(Gym.MaxNameLength);
            gym.Property(g => g.Plan).HasConversion<string>().HasMaxLength(20);
        });

        builder.Entity<User>(user =>
        {
            user.Property(u => u.DisplayName).HasMaxLength(User.MaxDisplayNameLength);
            user.HasOne<Gym>().WithMany().HasForeignKey(u => u.TenantId).OnDelete(DeleteBehavior.Restrict);
            user.HasOne<User>().WithMany().HasForeignKey(u => u.CoachId).OnDelete(DeleteBehavior.Restrict);
            user.HasOne<TrainingProgram>().WithMany().HasForeignKey(u => u.ActiveProgramId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Invitation>(invitation =>
        {
            invitation.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
            invitation.Property(i => i.TokenHash).HasMaxLength(Invitation.TokenHashLength);
            invitation.HasIndex(i => i.TokenHash).IsUnique();
            invitation.HasOne<Gym>().WithMany().HasForeignKey(i => i.TenantId).OnDelete(DeleteBehavior.Restrict);
            invitation.HasOne<User>().WithMany().HasForeignKey(i => i.InvitedById).OnDelete(DeleteBehavior.Restrict);
            invitation.HasOne<User>().WithMany().HasForeignKey(i => i.CoachId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Exercise>(exercise =>
        {
            exercise.Property(e => e.Name).HasMaxLength(Exercise.MaxNameLength);
            exercise.HasIndex(e => e.Name).IsUnique();
            exercise.HasData(CatalogueExercises.Seed);
        });

        builder.Entity<TrainingProgram>(program =>
        {
            program.ToTable("Programs");
            program.Property(p => p.Name).HasMaxLength(TrainingProgram.MaxNameLength);
            program.HasIndex(p => new { p.TenantId, p.CoachId });
            program.HasOne<Gym>().WithMany().HasForeignKey(p => p.TenantId).OnDelete(DeleteBehavior.Restrict);
            program.HasOne<User>().WithMany().HasForeignKey(p => p.CoachId).OnDelete(DeleteBehavior.Restrict);
            program.HasMany(p => p.Exercises).WithOne().HasForeignKey(e => e.ProgramId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TrainingProgramExercise>(exercise =>
        {
            exercise.ToTable("ProgramExercises");
            exercise.Property(e => e.SchemeKey).HasMaxLength(TrainingProgramExercise.MaxSchemeKeyLength);
            exercise.Property(e => e.Parameters).HasColumnType("jsonb");
            exercise.HasIndex(e => new { e.ProgramId, e.ExerciseId }).IsUnique().HasDatabaseName(TrainingProgramExercise.ProgramExerciseIndex);
            exercise.HasIndex(e => new { e.ProgramId, e.Position }).IsUnique().HasDatabaseName(TrainingProgramExercise.ProgramPositionIndex);
            exercise.HasOne<Gym>().WithMany().HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Restrict);
            exercise.HasOne<Exercise>().WithMany().HasForeignKey(e => e.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ClientExerciseState>(state =>
        {
            state.ToTable("ExerciseStates");
            state.Property(s => s.Target).HasPrecision(WeightPrecision, WeightScale);
            state.Property(s => s.Record).HasPrecision(WeightPrecision, WeightScale);
            state.Property(s => s.SchemeState).HasColumnType("jsonb");
            state.Property(s => s.Version).IsRowVersion();
            state.HasIndex(s => new { s.ClientId, s.ExerciseId }).IsUnique().HasDatabaseName(ClientExerciseState.ClientExerciseIndex);
            state.HasOne<Gym>().WithMany().HasForeignKey(s => s.TenantId).OnDelete(DeleteBehavior.Restrict);
            state.HasOne<User>().WithMany().HasForeignKey(s => s.ClientId).OnDelete(DeleteBehavior.Restrict);
            state.HasOne<Exercise>().WithMany().HasForeignKey(s => s.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Workout>(workout =>
        {
            workout.HasIndex(w => new { w.ClientId, w.ClientWorkoutId }).IsUnique().HasDatabaseName(Workout.ClientWorkoutIdIndex);
            workout.HasOne<Gym>().WithMany().HasForeignKey(w => w.TenantId).OnDelete(DeleteBehavior.Restrict);
            workout.HasOne<User>().WithMany().HasForeignKey(w => w.ClientId).OnDelete(DeleteBehavior.Restrict);
            workout.HasMany(w => w.Exercises).WithOne().HasForeignKey(e => e.WorkoutId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WorkoutExercise>(exercise =>
        {
            exercise.Property(e => e.Target).HasPrecision(WeightPrecision, WeightScale);
            exercise.Property(e => e.Record).HasPrecision(WeightPrecision, WeightScale);
            exercise.Property(e => e.Code).HasConversion<string>().HasMaxLength(20);
            exercise.HasIndex(e => new { e.WorkoutId, e.Position }).IsUnique();
            exercise.HasOne<Gym>().WithMany().HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Restrict);
            exercise.HasOne<Exercise>().WithMany().HasForeignKey(e => e.ExerciseId).OnDelete(DeleteBehavior.Restrict);
            exercise.HasMany(e => e.Sets).WithOne().HasForeignKey(s => s.WorkoutExerciseId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<WorkoutSet>(set =>
        {
            set.Property(s => s.Weight).HasPrecision(WeightPrecision, WeightScale);
            set.HasIndex(s => new { s.WorkoutExerciseId, s.Number }).IsUnique();
            set.HasOne<Gym>().WithMany().HasForeignKey(s => s.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<IdentityRole<Guid>>().HasData(Accounts.Roles.Seed);

        ApplyGymFilters(builder);
    }

    /// <summary>
    /// Gives every <see cref="IGymOwned"/> entity the filter
    /// <c>CurrentTenantId != null &amp;&amp; e.TenantId == CurrentTenantId</c>.
    /// </summary>
    private void ApplyGymFilters(ModelBuilder builder)
    {
        // A reference to this context's property, which EF Core re-reads for every query.
        var currentTenantId = Expression.Property(Expression.Constant(this), nameof(CurrentTenantId));

        foreach (var entityType in builder.Model.GetEntityTypes()
                     .Where(t => typeof(IGymOwned).IsAssignableFrom(t.ClrType)))
        {
            var entity = Expression.Parameter(entityType.ClrType, "e");
            var tenantId = Expression.Convert(Expression.Property(entity, "TenantId"), typeof(Guid?));
            var filter = Expression.AndAlso(
                Expression.NotEqual(currentTenantId, Expression.Constant(null, typeof(Guid?))),
                Expression.Equal(tenantId, currentTenantId));

            builder.Entity(entityType.ClrType).HasQueryFilter(Expression.Lambda(filter, entity));
        }
    }
}
