using System.ComponentModel.DataAnnotations;

namespace BookingSaaS.Models
{
    public class Room
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        public int Capacity { get; set; }

        public decimal PricePerNight { get; set; }

        // Навигационное свойство к бронированиям
        public List<Booking> Bookings { get; set; } = new();
    }
}