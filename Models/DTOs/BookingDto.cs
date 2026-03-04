using BookingSaaS.Models;
using System;
using System.Collections.Generic;

namespace BookingSaaS.Models.DTOs
{
    public class BookingDto
    {
        public int Id { get; set; }
        public int RoomId { get; set; }
        public string? RoomName { get; set; }
        public int UserId { get; set; }
        public string? UserEmail { get; set; } // берём Email вместо несуществующего Name
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public List<string> Services { get; set; } = new();
    }
}