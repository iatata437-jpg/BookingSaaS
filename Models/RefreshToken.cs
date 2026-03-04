using System;
using System.ComponentModel.DataAnnotations.Schema;
using BookingSaaS.Models; // <- обязательно, чтобы видеть User

namespace BookingSaaS.Models
{
    public class RefreshToken
    {
        public int Id { get; set; }
        public string Token { get; set; } = string.Empty;
        public DateTime ExpiryDate { get; set; }
        public bool IsRevoked { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!; // навигационное свойство
    }
}