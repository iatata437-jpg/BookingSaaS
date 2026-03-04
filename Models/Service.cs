using System.ComponentModel.DataAnnotations;

namespace BookingSaaS.Models
{
    public class Service
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        public decimal Price { get; set; }

        public List<Booking> Bookings { get; set; } = new();
    }
}