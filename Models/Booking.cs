using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BookingSaaS.Models
{
    public class Booking
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int RoomId { get; set; }

        // Навигация к Room, помечаем virtual для lazy loading (по желанию)
        [ForeignKey("RoomId")]
        public virtual Room? Room { get; set; }

        [Required]
        public int UserId { get; set; }

        [ForeignKey("UserId")]
        public virtual User? User { get; set; }

        [Required]
        public DateTime StartTime { get; set; }

        [Required]
        public DateTime EndTime { get; set; }

        // Навигация к Service, virtual для EF
        public virtual List<Service> Services { get; set; } = new();
    }
}