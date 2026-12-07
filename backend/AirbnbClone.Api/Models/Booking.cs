using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace AirbnbClone.Api.Models;

public class Booking
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    public DateTime CheckIn { get; set; }

    [Required]
    public DateTime CheckOut { get; set; }

    [Precision(18, 2)]
    public decimal TotalPrice { get; set; }

    public int GuestCount { get; set; } = 1;

    [MaxLength(30)]
    public string Status { get; set; } = "Confirmed"; // Pending, Confirmed, Cancelled

    public string? StripePaymentIntentId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Foreign Keys
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public Guid ListingId { get; set; }
    public Listing? Listing { get; set; }
}
