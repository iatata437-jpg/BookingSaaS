using BookingSaaS.Data;          // для AppDbContext
using BookingSaaS.Models;        // для Booking
using BookingSaaS.Models.DTOs;   // для BookingDto
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BookingSaaS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class BookingsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public BookingsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<BookingDto>>> GetBookings()
        {
            var bookings = await _context.Bookings
                .Include(b => b.Room)
                .Include(b => b.User)
                .Include(b => b.Services)
                .Select(b => new BookingDto
                {
                    Id = b.Id,
                    RoomId = b.RoomId,
                    RoomName = b.Room != null ? b.Room.Name : null,
                    UserId = b.UserId,
                    UserEmail = b.User != null ? b.User.Email : null, // исправлено
                    StartTime = b.StartTime,
                    EndTime = b.EndTime,
                    Services = b.Services.Select(s => s.Name).ToList()
                })
                .ToListAsync();

            return Ok(bookings);
        }
    }
}