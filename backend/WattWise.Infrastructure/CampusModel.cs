using Microsoft.EntityFrameworkCore;
using WattWise.Domain;

namespace WattWise.Infrastructure;

internal static class CampusModel
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<Building>().HasOne<Campus>().WithMany().HasForeignKey(x => x.CampusId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Campus>().ToTable("Campuses");

        builder.Entity<Campus>().HasIndex(x => x.Name).IsUnique();

        builder.Entity<Floor>().ToTable("Floors");
        builder.Entity<Floor>().HasOne<Building>().WithMany().HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Floor>().HasIndex(x => new { x.BuildingId, x.Level }).IsUnique();

        builder.Entity<Room>().ToTable("Rooms");
        builder.Entity<Room>().HasOne<Floor>().WithMany().HasForeignKey(x => x.FloorId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Room>().HasIndex(x => new { x.FloorId, x.Number }).IsUnique();

        builder.Entity<Equipment>().ToTable("Equipment");
        builder.Entity<Equipment>().HasOne<Room>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<TimetableSlot>().ToTable("TimetableSlots");
        builder.Entity<TimetableSlot>().HasOne<Room>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<OccupancyRecord>().ToTable("OccupancyRecords");
        builder.Entity<OccupancyRecord>().HasOne<Room>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<OccupancyRecord>().HasIndex(x => new { x.RoomId, x.Hour, x.Source }).IsUnique();

        builder.Entity<EnergyReading>().ToTable("EnergyReadings");
        builder.Entity<EnergyReading>().HasOne<Room>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<EnergyReading>().HasIndex(x => new { x.RoomId, x.Hour, x.Source }).IsUnique();

        builder.Entity<WeatherReading>().ToTable("WeatherReadings");
        builder.Entity<WeatherReading>().HasOne<Campus>().WithMany().HasForeignKey(x => x.CampusId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<WeatherReading>().HasIndex(x => new { x.CampusId, x.Hour }).IsUnique();

        builder.Entity<Recommendation>().ToTable("Recommendations");
        builder.Entity<Recommendation>().HasOne<Room>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<AnomalyAlert>().ToTable("AnomalyAlerts");
        builder.Entity<AnomalyAlert>().HasOne<Room>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AnomalyAlert>().HasIndex(x => new { x.RoomId, x.Hour, x.Source, x.Kind }).IsUnique();

        builder.Entity<Notification>().ToTable("Notifications");
        builder.Entity<Notification>().HasOne<Room>().WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);

        builder.Entity<NotificationReceipt>().ToTable("NotificationReceipts");
        builder.Entity<NotificationReceipt>().HasOne<Notification>().WithMany().HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<NotificationReceipt>().HasOne<WattWiseUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<NotificationReceipt>().HasIndex(x => new { x.NotificationId, x.UserId }).IsUnique();
        builder.Entity<Recommendation>().Property(x => x.Status).IsConcurrencyToken();
        builder.Entity<Notification>().HasIndex(x => x.EventKey).IsUnique();
        builder.Entity<ForecastEvaluation>().ToTable("ForecastEvaluations").HasIndex(x => x.CreatedAt);
    }
}
