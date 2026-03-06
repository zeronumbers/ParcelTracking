namespace ParcelTracking.Domain.Entities;

public class DeliveryConfirmation : AuditableEntity
{
    public int Id { get; set; }
    public int ParcelId { get; set; }
    public Parcel Parcel { get; set; } = null!;
    public string? ReceivedBy { get; set; }
    public string? DeliveryLocation { get; set; }
    public string? SignatureImage { get; set; }
    public DateTimeOffset DeliveredAt { get; set; }
}
